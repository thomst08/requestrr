
import {useMemo, useState} from "react";
import { Select } from "react-dropdown-select";

import {
  FormGroup,
} from "reactstrap";


function Dropdown(props) {
  const [selectedValues, setSelectedValues] = useState([{ name: "", value: 838738 }]);


  // With keepUnavailable, a value that is no longer in the list is left blank instead of being replaced by the first item
  const isValueSet = props.value !== undefined && props.value !== null && props.value !== "" && props.value !== -1;
  const matchingItems = props.items.filter(x => x.value === props.value);

  let newSelectedValues = matchingItems.length > 0 || (props.keepUnavailable && isValueSet) ? matchingItems : props.items.slice(0, 1);
  if (JSON.stringify(selectedValues) !== JSON.stringify(newSelectedValues))
    setSelectedValues(newSelectedValues);

  const disabled = useMemo(() => props.disabled, [props.disabled]);

  const onValueChange = (value) =>
    props.onChange(value);


  return (
    <FormGroup className={props.className}>
      <label
        className="form-control-label">
        {props.name}
      </label>

      <Select
        placeholder=""
        disabled={disabled}
        className="dropdown"
        options={props.items}
        values={selectedValues}
        labelField="name"
        valueField="value"
        searchable={false}
        clearable={false}
        onChange={(value) => {
          if (typeof (value) !== "undefined" && value.length > 0) {
            onValueChange(value[0].value);
          }
        }}
      />
    </FormGroup>
  );
}

export default Dropdown;